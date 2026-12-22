  <?php
class Model_Device extends Zend_Db_Table
{
    protected $_name = 'devices';
    protected $_primary = 'device_id'; 

    public function fetchDevEntries($dts = null)
    {
      /*SELECT dev.device_id, dev.caption,dev.addr,dev.com_port, COUNT(er.device_id)
        FROM devices as dev  
        LEFT JOIN `errors` as er ON er.device_id = dev.device_id 
        GROUP by dev.device_id 
	ORDER BY dev.caption       */
        $sql = $this->getAdapter()->select()
		                  ->from(array('dev' => $this->_name))
                                  ->joinLeft(array('er'  => 'errors'), 'er.device_id = dev.device_id',array('COUNT(er.device_id)'))
                                  ->group('dev.device_id')
                                  ->order('dev.order');
//	echo $sql->__toString(); 
//	Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
        return $this->getAdapter()->query($sql)->fetchAll();
    }
      public function fetchDevices($dts = null)
    {
      if (date('d',strtotime($dts))== 1)
      {
         $dts1 = strtotime("-1 day",strtotime($dts));
       //  echo date('Y-m-1 00:00:00', $dts1);
      }
      else
     {
           $dts1 = strtotime($dts);
     }
    $sql = "select c.device_id AS device_id,
     c.caption AS caption,
		 c.addr AS addr,
		 c.com_port as com_port,
		 c.speed as speed,
		 c.parity as parity,
		 c.password as password,
		 c.ktu as ktu,
		 c.kti as kti,
		 c.klf as klf,
		 c.cnst as cnst,
		 c.stop_dev as stop_dev,
		 IFNULL(ERR1.error_message,'') AS error,
		 IFNULL(ENRG1.an,'-') AS an,
		 IFNULL(ENRG1.ap,'-') AS ap,
		 IFNULL(ENRG1.rn,'-') AS rn,
		 IFNULL(ENRG1.rp,'-') AS rp, 
		 IFNULL(ENRG1.dts,'-') as dts,
		 IFNULL(POW.ap,0)+IFNULL(c.cnst* 24*datediff('".date('Y-m-d 00:00:00',strtotime($dts))."','".date('Y-m-01 00:00:00',$dts1)."'),0)  AS sum_ap
FROM  coms dd   inner join 
      devices c   on c.com_port = dd.comport and c.active = 'y'
     LEFT JOIN 
(SELECT device_id,error_message
 from errors  
 WHERE datetimestamp='".$dts."') ERR1 ON c.device_id = ERR1.device_id LEFT JOIN 
 (SELECT device_id,ap,an,rp,rn,TIME_FORMAT(datetimestamp,'%H:%i:%s') as dts
 from energy
 WHERE inquiry_datetimestamp = '".$dts."') ENRG1 ON c.device_id = ENRG1.device_id  LEFT JOIN 
(
SELECT device_id,
       SUM(ap) AS ap
FROM 
(SELECT c.device_id AS device_id,
        min(e.datetimestamp) AS datetimestamp,
		  avg(e.ap*c.klf) AS ap
FROM devices c, power e
WHERE e.device_id = c.device_id AND
		e.datetimestamp >='".date('Y-m-01 00:00:00',$dts1)."' AND
		e.datetimestamp < '".date('Y-m-d 00:00:00',strtotime($dts))."'
group by c.device_id,
         DATE_FORMAT(e.datetimestamp,'%Y'),
         DATE_FORMAT(e.datetimestamp,'%m'),
         DATE_FORMAT(e.datetimestamp,'%d'),
         DATE_FORMAT(e.datetimestamp,'%H')
) POW1 
GROUP BY device_id
) POW ON POW.device_id = c.device_id
 ORDER BY dd.order,c.order ";
                                
    //  echo $sql;

      return $this->getAdapter()->query($sql)->fetchAll();
    }
    public function getDevNameById($id)
    {
	$sql = $this->select()
                    ->from($this->_name)
                    ->where("device_id=$id");
        /*echo $sql->__toString();*/
        $row = $this->fetchRow($sql);
        return $row['caption'];
    }
    public function getDevEntriesById($id)
    {
	  $sql = $this->select()
                    ->from($this->_name)
                    ->where("device_id=$id");
        /*echo $sql->__toString();*/
        $row = $this->fetchRow($sql);
        
        return $row;      
    }
    public function getDevKlfById($id)
    {
	$sql = $this->select()
                    ->from($this->_name)
                    ->where("device_id=$id");
        /*echo $sql->__toString();*/
        $row = $this->fetchRow($sql);
        return ($row['klf']==1 ? '' : ' (κο = '.number_format($row['klf'],2).')');
    }
    public function fetchDevEntriesByGroup($dts = null,$grp)
    {
        $sql = $this->getAdapter()->select()
		                  ->from(array('dev' => $this->_name))
                                  ->joinLeft(array('er'  => 'errors'), 'er.device_id = dev.device_id',array('COUNT(er.device_id)'))
                                  ->joinLeft(array('dtg' => 'dev_to_grop'),'dtg.device_id = dev.device_id')
                                  ->where('dtg.group_id = ?',$grp)
                                  ->group('dev.device_id')
                                  ->order('dev.order');
	//echo $sql->__toString(); 
	//Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
        return $this->getAdapter()->query($sql)->fetchAll();
    }

    public function getPower($dts,$id,$elv)
    {
      //  $Y = date('Y',strtotime($dts));
        if ($elv=='cosf') {
           $sr_elv = 'avg(case when sqrt(pwr.ap*pwr.ap+pwr.rp*pwr.rp)=0 then 0 else pwr.ap/sqrt(pwr.ap*pwr.ap+pwr.rp*pwr.rp) end )';
        }
        else {
            $sr_elv = 'avg(pwr.'.$elv.'*dev.klf+ dev.cnst)';
        }
        $sql = $this->getAdapter()->select()
		                  ->from(array('pwr'=>'power'),array('dts'=>'min(pwr.datetimestamp)', $elv =>$sr_elv, 'device_id'=>'pwr.device_id'))
                                  ->joinInner(array('dev'=> $this->_name),'pwr.device_id = dev.device_id',array())
                                  ->where("pwr.device_id=$id")
                                  ->where("DATE_FORMAT(pwr.datetimestamp,'%Y') =".date('Y',strtotime($dts)))
                                  ->where("DATE_FORMAT(pwr.datetimestamp,'%m') =".date('m',strtotime($dts)))
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%Y')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%m')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%d')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%H')")
                                  ->order('pwr.datetimestamp');
 	//Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
      //echo $sql->__toString();

      return $this->getAdapter()->query($sql)->fetchAll();
    }
    public function getPowerDay($dts,$id,$elv)
    {
        if ($elv=='cosf') {
           $sr_elv = 'avg(case when (abs(pwr.ap)+abs(pwr.an)+abs(pwr.rp)+abs(pwr.rn))=0 then 0 else abs(pwr.ap)/(abs(pwr.ap)+abs(pwr.an)+abs(pwr.rp)+abs(pwr.rn)) end )';
        }
        else {
            $sr_elv = 'avg(pwr.'.$elv.'*dev.klf+(case when pwr.'.$elv.'=0 then 0 else dev.cnst end ))';
        }
        $sql = $this->getAdapter()->select()
		                  ->from(array('pwr'=>'power'),array('dts'=>'min(pwr.datetimestamp)', $elv =>$sr_elv, 'device_id'=>'pwr.device_id'))
                                  ->joinInner(array('dev'=> $this->_name),'pwr.device_id = dev.device_id',array())
                                  ->where("pwr.device_id=$id")
                                  ->where("DATE_FORMAT(pwr.datetimestamp,'%Y') =".date('Y',strtotime($dts)))
                                  ->where("DATE_FORMAT(pwr.datetimestamp,'%m') =".date('m',strtotime($dts)))
                                  ->where("DATE_FORMAT(pwr.datetimestamp,'%d') =".date('d',strtotime($dts)))
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%Y')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%m')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%d')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%H')")
                                  ->order('pwr.datetimestamp');
      //echo $sql->__toString();
      return $this->getAdapter()->query($sql)->fetchAll();
    }
}
 
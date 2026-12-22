<?php
class Model_Arenda extends Zend_Db_Table
{

    protected $_name = 'Arenda';
  
 
    public function getPower($dts)
    {
//       $dts1 = $dts;
//       if (date('m',strtotime($dts))!= date('m'))
//       {
//       $dts1 = date('Y-m').'-01';}
//       //echo date('Y-m').'-01';}
//          $sql = $this->getAdapter()->select()
// 		                  ->from(array('grp' => $this->_name),array('dts'=>'min(pwr.datetimestamp)', 'ap'=>'avg(pwr.ap*dev.klf+(case when pwr.ap=0 then 0 else dev.cnst end ))*dtg.koe', 'pwr.device_id','grp.tabid'))
//                                   ->joinLeft(array('dtg' => 'dev_to_tab'), 'grp.tabid  = dtg.tabid',array())
//                                   ->joinInner(array('dev'=>'devices'),'dtg.device_id = dev.device_id',array())
//                                   ->joinLeft(array('pwr'  => 'power'), 'dtg.device_id = pwr.device_id',array())
//                                  // ->where("grp.tabid=$id")
//                                  ->where("pwr.datetimestamp < '".date('Y-m-d',strtotime($dts))."'")
//                                   ->where("DATE_FORMAT(pwr.datetimestamp,'%Y') =".date('Y',strtotime($dts)))
//                                   ->where("DATE_FORMAT(pwr.datetimestamp,'%m') =".date('m',strtotime($dts)))
//                                   ->group('grp.tabid')
//                                   ->group('pwr.device_id')
//                                   ->group("DATE_FORMAT(pwr.datetimestamp,'%Y')")
//                                   ->group("DATE_FORMAT(pwr.datetimestamp,'%m')")
//                                   ->group("DATE_FORMAT(pwr.datetimestamp,'%d')")
//                                   ->group("DATE_FORMAT(pwr.datetimestamp,'%H')")
//                                 
//                                   ->order('pwr.datetimestamp')
//                                     ->order('grp.tabid');
      $sql = " select grp.tabid as tabid,grp.caption as caption,ifnull(sum(m.ap),'-') as ap
from arenda AS grp
      LEFT JOIN (SELECT min(pwr.datetimestamp) AS dts, 
       avg(pwr.ap*dev.klf+(case when pwr.ap=0 then 0 else dev.cnst end ))*dtg.koe AS ap,
		 pwr.device_id as device_id,
		 grp.tabid as tabid 
FROM arenda AS grp 
      inner JOIN dev_to_arenda AS dtg ON grp.tabid = dtg.tabid 
		INNER JOIN devices AS dev ON dtg.device_id = dev.device_id 
		LEFT JOIN power AS pwr ON dtg.device_id = pwr.device_id 
WHERE  DATE_FORMAT(pwr.datetimestamp,'%Y') =".date('Y',strtotime($dts))." AND DATE_FORMAT(pwr.datetimestamp,'%m') =".date('m',strtotime($dts))." AND DATE_FORMAT(pwr.datetimestamp,'%d') =".date('d',strtotime($dts))." 
GROUP BY grp.tabid, 
         pwr.device_id, 
			 DATE_FORMAT(pwr.datetimestamp,'%Y'), 
			 DATE_FORMAT(pwr.datetimestamp,'%m'), 
			 DATE_FORMAT(pwr.datetimestamp,'%d'),
			 DATE_FORMAT(pwr.datetimestamp,'%H') 
ORDER BY `grp`.`tabid` ASC, `pwr`.`datetimestamp` ASC) as m ON grp.tabid = m.tabid
group by  grp.tabid";
                                
     // echo $sql;

      return $this->getAdapter()->query($sql)->fetchAll();
    }

}
 
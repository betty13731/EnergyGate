<?php
class Model_Group extends Zend_Db_Table
{

    protected $_name = 'groups';

    public function fetchEntries($params)
    {
      	if (!empty($params)) {
                    
         $sql = $this->getAdapter()->select()
		                  ->from(array('gr' => $this->_name))
                                  ->joinLeft(array('dtg' => 'dev_to_grop'), 'dtg.group_id  = gr.group_id',array('COUNT(dtg.device_id)'))
                                  //->joinLeft(array('er'  => 'errors'), 'er.device_id = dtg.device_id',array('COUNT(er.device_id)'))
                                  ->where('gr.group_id IN (?)', $params)
                                  ->group('gr.group_id')
                                  ->order('gr.order');
        }
        else
        {
         $sql = $this->getAdapter()->select()
		                  ->from(array('gr' => $this->_name))
                                  ->joinLeft(array('dtg' => 'dev_to_grop'), 'dtg.group_id  = gr.group_id',array('COUNT(dtg.device_id)'))
                                  //->joinLeft(array('er'  => 'errors'), 'er.device_id = dtg.device_id',array('COUNT(er.device_id)')
                                  ->group('gr.group_id')
                                  ->order('gr.order');
        }                          
                       
	//echo $sql->__toString(); 
	//Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
        return $this->getAdapter()->query($sql)->fetchAll();

    }
    public function getPower($dts,$id)
    {
        $Y = date('Y',strtotime($dts));
        $sql = $this->getAdapter()->select()
		                  ->from(array('grp' => $this->_name),array('dts'=>'min(pwr.datetimestamp)', 'ap'=>'avg(pwr.ap*dev.klf+ dev.cnst)*dtg.k', 'pwr.device_id'))
                                  ->joinLeft(array('dtg' => 'dev_to_grop'), 'grp.group_id  = dtg.group_id',array())
                                  ->joinInner(array('dev'=>'devices'),'dtg.device_id = dev.device_id',array())
                                  ->joinLeft(array('pwr'  => 'power'), 'dtg.device_id = pwr.device_id',array())
                                  ->where("grp.group_id=$id")
                                  ->where("DATE_FORMAT(pwr.datetimestamp,'%Y') =".date('Y',strtotime($dts)))
                                  ->where("DATE_FORMAT(pwr.datetimestamp,'%m') =".date('m',strtotime($dts)))
                                  ->group('pwr.device_id')
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%Y')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%m')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%d')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%H')")
                                  ->order('pwr.datetimestamp');
     // echo $sql->__toString();

      return $this->getAdapter()->query($sql)->fetchAll();
    }
      public function getPowerDay($dts,$id)
    {
      
        $sql = $this->getAdapter()->select()
		                  ->from(array('grp' => $this->_name),array('dts'=>'min(pwr.datetimestamp)', 'ap'=>'avg(pwr.ap*dev.klf+ dev.cnst)*dtg.k', 'pwr.device_id'))
                                  ->joinLeft(array('dtg' => 'dev_to_grop'), 'grp.group_id  = dtg.group_id',array())
                                  ->joinInner(array('dev'=>'devices'),'dtg.device_id = dev.device_id',array())
                                  ->joinLeft(array('pwr'  => 'power'), 'dtg.device_id = pwr.device_id',array())
                                  ->where("grp.group_id=$id")
                                  ->where("DATE_FORMAT(pwr.datetimestamp,'%Y') =".date('Y',strtotime($dts)))
                                  ->where("DATE_FORMAT(pwr.datetimestamp,'%m') =".date('m',strtotime($dts)))
                                  ->where("DATE_FORMAT(pwr.datetimestamp,'%d') =".date('d',strtotime($dts)))
                                  ->group('pwr.device_id')
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%Y')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%m')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%d')")
                                  ->group("DATE_FORMAT(pwr.datetimestamp,'%H')")
                                  ->order('pwr.datetimestamp');
     // echo $sql->__toString();

      return $this->getAdapter()->query($sql)->fetchAll();
    }
        public function getGroupNameById($id)
    {
	$sql = $this->select()
                    ->from($this->_name)
                    ->where("group_id=$id");
        /*echo $sql->__toString();*/
        $row = $this->fetchRow($sql);
        return $row['caption'];
    }
 public function getKlfByGrp($id)
    {
	$sql = $this->getAdapter()->select()
		                  ->from(array('dtg' => 'dev_to_grop'),array('klf'=>'avg(dev.klf)'))
                                  ->joinInner(array('dev'=>'devices'),'dtg.device_id = dev.device_id',array())
                                  ->where("dtg.group_id=$id");
        $row=$this->getAdapter()->query($sql)->fetchObject();
         return ($row->klf==1 ? '' : ' (κο = '.number_format($row->klf,2).')'); 
  }      

}
 
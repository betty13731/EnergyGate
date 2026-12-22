<?php
class Model_Zone extends Zend_Db_Table
{

    protected $_name = 'time_zone';
    protected $_primary = array('timezone_id');

    public function fetchEntries($dts)
    {
        $sql = $this->getAdapter()->select()
		                  ->from(array('z' => 'zones'))
                                  ->joinLeft(array('tz'  => $this->_name), 'z.zone_id = tz.zone_id')
                                  ->where('tz.month_t = ?',date('m',strtotime($dts)))
                                  ->where('tz.year_t = ?',date('Y',strtotime($dts)))
                                  ->order('z.zone_id')
                                  ->order('tz.time_beg');
	//echo $sql->__toString(); 
        return $this->getAdapter()->query($sql)->fetchAll();

    }

     public function fetchZones()
    {
        $sql = $this->getAdapter()->select()
		                  ->from(array('zones'),array('zone_id','caption'))
                                  ->order('zone_id');
	//echo $sql->__toString(); 
        return $this->getAdapter()->fetchPairs($sql);

    }

}